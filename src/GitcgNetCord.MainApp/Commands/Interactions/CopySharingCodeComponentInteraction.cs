using GitcgNetCord.Core.Localization;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class CopySharingCodeComponentInteraction
{
    public const string BaseCustomId = "copy-sharing-code";
    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    public static string GetCustomId(string sharingCode)
        => $"{BaseCustomId}:{sharingCode}";

    public static async Task ExecuteAsync(
        ButtonInteractionContext context,
        string sharingCode
    )
    {
        await context.Interaction.SendResponseAsync(
            callback: InteractionCallback.Message(
                new InteractionMessageProperties()
                    .WithContent(sharingCode)
                    .WithFlags(MessageFlags.Ephemeral)
            )
        );
    }

    public static IButtonProperties
        CreateCopySharingCodeButton(
            string sharingCode,
            IBotLocalizer? localizer = null,
            string? locale = null
        )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);
        return new ButtonProperties(
            customId: GetCustomId(sharingCode),
            emoji: EmojiProperties.Standard("📋"),
            label: loc.Get(resolvedLocale, "deck.copy_code"),
            style: ButtonStyle.Secondary);
    }
}