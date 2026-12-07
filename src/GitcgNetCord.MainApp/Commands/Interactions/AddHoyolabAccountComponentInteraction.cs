using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class AddHoyolabAccountComponentInteraction
{
    public const string CustomId = "add-hoyolab-account";
    public const string PostCustomId = "post-hoyolab-account";
    public const string WebLoginStartCustomId = "add-hoyolab-web-login";
    public const string ManualTokenModalCustomId = "add-hoyolab-manual-modal";

    public static ModalProperties CreateModal() =>
        new(
            customId: PostCustomId,
            title: "Hoyolab account"
        )
        {
            new LabelProperties(
                label: "Hoyolab user ID (ltuid_v2)",
                component: new TextInputProperties(
                    customId: "hoyolab-user-id",
                    style: TextInputStyle.Short
                )
                {
                    MaxLength = 10,
                    Placeholder = "ltuid_v2"
                }
            ),
            new LabelProperties(
                label: "Hoyolab token (ltoken_v2)",
                component: new TextInputProperties(
                    customId: "token",
                    style: TextInputStyle.Paragraph)
                {
                    MaxLength = 255,
                    Placeholder = "v2_..."
                }
            )
        };

    public static InteractionCallbackProperties BuildAddAccountEntryCallback(HoyolabWebAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.TryGetPublicBaseUri(out _))
        {
            return InteractionCallback.Modal(CreateModal());
        }

        return InteractionCallback.Message(new InteractionMessageProperties
        {
            Content =
                "Choose how to link your HoYoLAB account:\n" +
                "• **Login with Password (Web)** — Recommended for mobile/non-desktop users with a HoYoLAB username/email and password.\n" +
                "• **Enter Token Manually** — Required if you sign in to HoYoLAB with Google, Apple, or social accounts.",
            Components =
            [
                new ActionRowProperties
                {
                    new ButtonProperties(
                        customId: WebLoginStartCustomId,
                        label: "Login with Password (Web)",
                        style: ButtonStyle.Primary
                    ),
                    new ButtonProperties(
                        customId: ManualTokenModalCustomId,
                        label: "Enter Token Manually",
                        style: ButtonStyle.Secondary
                    )
                }
            ],
            Flags = MessageFlags.Ephemeral
        });
    }

    public static async Task ExecuteAsync(
        IOptions<HoyolabWebAuthOptions> webAuthOptions,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            BuildAddAccountEntryCallback(webAuthOptions.Value)
        );
    }

    public static async Task OpenManualModalAsync(
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.Modal(CreateModal())
        );
    }

    public static async Task StartWebLoginAsync(
        IOptions<HoyolabWebAuthOptions> webAuthOptions,
        HoyolabWebAuthSessionStore sessionStore,
        ButtonInteractionContext context
    )
    {
        var options = webAuthOptions.Value;
        if (!options.TryGetPublicBaseUri(out var baseUri) || baseUri is null)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Modal(CreateModal())
            );
            return;
        }

        var rateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(context.User.Id);
        if (!rateLimit.Allowed)
        {
            var waitMinutes = Math.Max(1, (int)Math.Ceiling((rateLimit.RetryAfter ?? TimeSpan.FromMinutes(1)).TotalMinutes));
            var (content, row) = BuildRateLimitedPayload(waitMinutes);
            await context.Interaction.SendResponseAsync(
                InteractionCallback.ModifyMessage(message =>
                {
                    message.Content = content;
                    message.Components = [row];
                })
            );
            return;
        }

        var session = await sessionStore.CreateSessionAsync(
            discordUserId: context.User.Id,
            applicationId: context.Interaction.ApplicationId,
            interactionToken: context.Interaction.Token
        );

        var loginUrl = BuildWebLoginUrl(baseUri, session.SessionId);
        var (readyContent, readyRow) = BuildWebLoginReadyPayload(loginUrl, options.SessionTtlMinutes);

        await context.Interaction.SendResponseAsync(
            InteractionCallback.ModifyMessage(message =>
            {
                message.Content = readyContent;
                message.Components = [readyRow];
            })
        );
    }

    internal static string BuildWebLoginUrl(Uri baseUri, string sessionId) =>
        new Uri(baseUri, $"auth/hoyolab?session={Uri.EscapeDataString(sessionId)}").ToString();

    internal static (string Content, ActionRowProperties Row) BuildRateLimitedPayload(int waitMinutes)
    {
        var content = $"You have reached the HoYoLAB login attempt limit. Please wait about {waitMinutes} minute(s) before trying again, or use **Enter Token Manually**.";
        var row = new ActionRowProperties
        {
            new ButtonProperties(
                customId: ManualTokenModalCustomId,
                label: "Enter Token Manually",
                style: ButtonStyle.Secondary
            )
        };
        return (content, row);
    }

    internal static (string Content, ActionRowProperties Row) BuildWebLoginReadyPayload(string loginUrl, int sessionTtlMinutes)
    {
        var content =
            $"Open the secure single-use link below to sign in to HoYoLAB (expires in **{sessionTtlMinutes} minutes**).\n" +
            "• Your password is used transiently in memory only and is never stored or sent through Discord.\n" +
            "• If you sign in with Google, Apple, or social accounts, choose **Enter Token Manually** instead.";
        var row = new ActionRowProperties
        {
            new LinkButtonProperties(loginUrl, "Open HoYoLAB Login Page"),
            new ButtonProperties(
                customId: ManualTokenModalCustomId,
                label: "Enter Token Manually",
                style: ButtonStyle.Secondary
            )
        };
        return (content, row);
    }

    public static async Task PostAsync(
        IServiceProvider serviceProvider,
        ModalInteractionContext context
    )
    {
        var hoyolabUserId = context.GetTextInputValue("hoyolab-user-id")?.Trim();
        var token = context.GetTextInputValue("token")?.Trim();

        if (string.IsNullOrWhiteSpace(hoyolabUserId) || string.IsNullOrWhiteSpace(token))
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Please provide both Hoyolab user ID and token.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await AddHoyolabAccountSlashCommand.ExecuteCoreAsync(
            serviceProvider, context, hoyolabUserId, token
        );
    }
}
