using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using System.Collections.Immutable;
using Color = System.Drawing.Color;
using IDeckImageCreationService = GitcgSharp.Shared.ImageCreators.Deck.Abstractions.IDeckImageCreationService;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class DeckSlashCommand
{
    public static async Task ExecuteAsync(
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        IServiceProvider serviceProvider,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Deck sharing code. The sharing code can get from the game/hoyolab.",
                AutocompleteProviderType = typeof(SharingCodeAutocompleteProvider)
            )
        ]
        string sharingCode,
        [
            SlashCommandParameter(
                Description = "Decode deck code type. Default: `ImageGameBackground`."
            )
        ]
        SharingDecodeType type = SharingDecodeType.ImageGameBackground,
        [
            SlashCommandParameter(
                Description = "Validation rule. Default: `Playable`."
            )
        ]
        SharingCodeValidationRuleType validationRule = SharingCodeValidationRuleType.Playable,
        [
            SlashCommandParameter(
                Description = "Language. Defaults to your bot language.",
                AutocompleteProviderType = typeof(LanguageAutocompleteProvider)
            )
        ]
        string? lang = null
    )
    {
        switch (sharingCode)
        {
            case "hoyolab-accounts":
                await HoyolabAccountsSlashCommand
                    .ExecuteAsync(serviceProvider, context);
                return;
            case "account-decks":
                await ExecuteAccountDecksAsync(serviceProvider, context);
                return;
        }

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

        var appEmojis = await context.Client.Rest
            .GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var renderResult = await DecodeAndRenderDeckAsync(
            decoder,
            deckImageCreatorCollection,
            sharingCode,
            type,
            validationRule,
            effectiveLang,
            emojis
        );

        if (!renderResult.Success)
        {
            await context.Interaction.ModifyResponseAsync(message => message
                .AddEmbeds(new EmbedProperties()
                    .WithTitle(localizer.Get(locale, "deck.invalid_code"))
                    .WithDescription(renderResult.ErrorMessage!)
                    .WithColor(Color.Red.ToNetCordColor())
                )
            );
            return;
        }

        await using var stream = renderResult.ImageStream!;
        const string deckImageFileName = "deck.png";
        const string deckImageUrl = $"attachment://{deckImageFileName}";

        await context.Interaction.ModifyResponseAsync(message => message
            .WithFlags(MessageFlags.IsComponentsV2)
            .AddAttachments(new AttachmentProperties(
                fileName: deckImageFileName,
                stream: stream
            ))
            .AddComponents(
                [
                    new ComponentContainerProperties()
                        .WithAccentColor(Color.Purple.ToNetCordColor())
                        .AddComponents(
                            new TextDisplayProperties(
                                $"""
                                 ## {renderResult.Title}
                                 """
                            ),
                            new MediaGalleryProperties().AddItems(
                                new MediaGalleryItemProperties(
                                    new ComponentMediaProperties(deckImageUrl))
                            ),
                            new TextDisplayProperties(
                                $"`{sharingCode}`"
                            ),
                            new ActionRowProperties([
                                CopySharingCodeComponentInteraction
                                    .CreateCopySharingCodeButton(sharingCode)
                            ])
                        )
                ]
            )
        );
    }

    internal sealed class DeckDecodeRenderResult(
        bool success,
        string? title,
        Stream? imageStream,
        string? errorMessage
    ) : IAsyncDisposable
    {
        public bool Success { get; } = success;
        public string? Title { get; } = title;
        public Stream? ImageStream { get; } = imageStream;
        public string? ErrorMessage { get; } = errorMessage;

        public async ValueTask DisposeAsync()
        {
            if (ImageStream != null)
            {
                await ImageStream.DisposeAsync();
            }
        }
    }

    internal static async Task<DeckDecodeRenderResult> DecodeAndRenderDeckAsync(
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        string sharingCode,
        SharingDecodeType type,
        SharingCodeValidationRuleType validationRule,
        string lang,
        IReadOnlyDictionary<string, NetCord.ApplicationEmoji> emojis
    )
    {
        var decodeResult = await decoder.DecodeAsync(
            sharingCode: sharingCode,
            validationRule: validationRule,
            lang: lang
        );

        if (decodeResult.Validate.Failed)
        {
            var failures = string.Join(
                separator: '\n',
                values: decodeResult.Validate.Failures
            );

            return new DeckDecodeRenderResult(false, null, null, failures);
        }

        var deck = decodeResult.Deck;

        var deckEmojisString = string.Join(
            separator: " ",
            values: deck.RoleCards.Select(x => emojis.GetEmojiOrFallback(x.Basic.ItemId.ToString()))
        );
        var roleCardsString = string.Join(
            separator: ", ",
            values: deck.RoleCards.Select(x => x.Basic.Name)
        );

        if (!type.IsCreateImageType())
        {
            throw new NotImplementedException();
        }

        IDeckImageCreationService deckImageCreator = type switch
        {
            SharingDecodeType.ImageGameBackground => deckImageCreatorCollection.GameBackground,
            SharingDecodeType.ImageSimplest => deckImageCreatorCollection.Simplest,
            SharingDecodeType.ImageGenshincards => deckImageCreatorCollection.Genshincards,
            _ => throw new NotImplementedException()
        };

        var stream = await deckImageCreator.CreateImageAsync(deck);
        return new DeckDecodeRenderResult(
            true,
            $"{deckEmojisString} - {roleCardsString}",
            stream,
            null
        );
    }

    private static async Task ExecuteAccountDecksAsync(
        IServiceProvider serviceProvider,
        ApplicationCommandContext context
    )
    {
        var hoyolab = serviceProvider
            .GetRequiredService<HoyolabHttpClientService>();
        var deckAccountService = serviceProvider
            .GetRequiredService<HoyolabDeckAccountService>();
        var activeHoyolabAccountService = serviceProvider
            .GetRequiredService<ActiveHoyolabAccountService>();

        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var hoyolabAccount = await activeHoyolabAccountService
            .GetActiveHoyolabAccountAsync(
                discordUserId: context.User.Id
            );

        if (hoyolabAccount == null)
            return;

        var authorize = new HoyolabAuthorize(
            HoyolabUserId: hoyolabAccount.HoyolabUserId,
            Token: hoyolabAccount.Token
        );

        var deckListResult = await deckAccountService
            .GetDeckListAsync(
                authorize: authorize,
                hoyolabAccount.GameRoleId,
                hoyolabAccount.Region
            );

        var appEmojis = await context.Client.Rest
            .GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        await context.Interaction.ModifyResponseAsync(message => message
            .AddComponents(
                new StringMenuProperties(
                        customId: SelectDecksComponentInteraction.CustomId
                    ).AddOptions(
                        deckListResult.DeckList.Select((deck, index) =>
                        {
                            var rolesDisplay = string.Join(
                                separator: ", ",
                                deck.AvatarCards.Select(y => y.Name)
                            );

                            var option = new StringMenuSelectOptionProperties(
                                    label: LimitLength($"{index + 1}. {deck.Name}"),
                                    value: deck.ShareCode
                                )
                                .WithDescription(LimitLength(rolesDisplay));

                            var firstCardId = deck.AvatarCards.FirstOrDefault()?.Id.ToString();
                            if (!string.IsNullOrEmpty(firstCardId) && emojis.TryGetValue(firstCardId, out var appEmoji))
                            {
                                option.WithEmoji(EmojiProperties.Custom(appEmoji.Id));
                            }

                            return option;
                        })
                    )
                    .WithMaxValues(Math.Min(deckListResult.DeckList.Count, 5))
            )
        );
    }

    private static string LimitLength(ReadOnlySpan<char> name)
    {
        return name.Length <= 100 ? name.ToString() : $"{name[..97]}...";
    }
}