using System.Net;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient;
using Microsoft.EntityFrameworkCore;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ComponentInteractions;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class DashboardComponentInteraction
{
    private const string DmBlockedMessage =
        "Cannot send Direct Messages to you. Please enable 'Allow direct messages from server members' in your Discord privacy settings and try again.";

    public static async Task NavigateAsync(
        UserDashboardService dashboardService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        StringMenuInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var view = Enum.TryParse<UserDashboardView>(context.SelectedValues.FirstOrDefault(), out var parsed)
            ? parsed
            : UserDashboardView.Overview;

        await RenderDashboardInPlaceAsync(dashboardService, context, view, localeResolver: localeResolver, localizer: localizer);
    }

    public static async Task SelectLanguageAsync(
        UserDashboardService dashboardService,
        DiscordUserService userService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        StringMenuInteractionContext context,
        ulong ownerUserId,
        int viewIndex
    )
    {
        var currentLocale = await localeResolver.ResolveInteractionAsync(
            context.User.Id,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        if (ownerUserId != context.User.Id)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = localizer.Get(currentLocale, "common.unauthorized_interaction"),
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var view = Enum.IsDefined(typeof(UserDashboardView), viewIndex)
            ? (UserDashboardView)viewIndex
            : UserDashboardView.Overview;

        var selectedValue = context.SelectedValues.FirstOrDefault();
        var result = await SelectLanguageCoreAsync(
            userService,
            localeResolver,
            localizer,
            ownerUserId,
            context.User.Id,
            selectedValue,
            context.Interaction.GuildId,
            context.Interaction.UserLocale
        );

        await RenderDashboardInPlaceAsync(
            dashboardService,
            context,
            view,
            statusNotice: result.Notice,
            localeResolver: localeResolver,
            localizer: localizer
        );
    }

    internal static async Task<(bool Success, string ResolvedLocale, string Notice)> SelectLanguageCoreAsync(
        DiscordUserService userService,
        IBotLocaleResolver localeResolver,
        IBotLocalizer localizer,
        ulong ownerUserId,
        ulong interactingUserId,
        string? selectedValue,
        ulong? guildId,
        string? interactionLocale,
        CancellationToken cancellationToken = default
    )
    {
        var currentLocale = await localeResolver.ResolveInteractionAsync(
            interactingUserId,
            guildId,
            interactionLocale,
            cancellationToken
        );

        if (ownerUserId != interactingUserId)
        {
            return (false, currentLocale, localizer.Get(currentLocale, "common.unauthorized_interaction"));
        }

        if (!BotLocale.TryNormalizePreference(selectedValue, out var normalized))
        {
            return (false, currentLocale, localizer.Get(currentLocale, "common.invalid_locale"));
        }

        await userService.SetPreferredLocaleAsync(ownerUserId, normalized, cancellationToken);
        await localeResolver.InvalidateUserAsync(ownerUserId, cancellationToken);

        var updatedLocale = await localeResolver.ResolveInteractionAsync(
            ownerUserId,
            guildId,
            interactionLocale,
            cancellationToken
        );

        var label = BotLocale.GetDisplayLabel(normalized, localizer, updatedLocale);
        var notice = localizer.Format(updatedLocale, "locale.updated_user", ("language", label));
        return (true, updatedLocale, notice);
    }

    public static async Task RefreshAsync(
        UserDashboardService dashboardService,
        ButtonInteractionContext context,
        int viewIndex
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);
        var view = Enum.IsDefined(typeof(UserDashboardView), viewIndex)
            ? (UserDashboardView)viewIndex
            : UserDashboardView.Overview;

        await RenderDashboardInPlaceAsync(dashboardService, context, view);
    }

    public static async Task SwitchAccountAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        HoyolabAccountService accountService,
        StringMenuInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var selectedUid = context.SelectedValues.FirstOrDefault() ?? string.Empty;
        var result = await HoyolabAccountsSlashCommand.SwitchActiveAccountCoreAsync(
            activeAccountService,
            accountService,
            context.User.Id,
            selectedUid
        );

        await RenderDashboardInPlaceAsync(
            dashboardService,
            context,
            UserDashboardView.Accounts,
            statusNotice: result.Message
        );
    }

    public static async Task ToggleDailySnapshotAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        AppDbContext dbContext,
        ButtonInteractionContext context,
        int viewIndex
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var view = Enum.IsDefined(typeof(UserDashboardView), viewIndex)
            ? (UserDashboardView)viewIndex
            : UserDashboardView.Snapshots;

        var (_, notice) = await ToggleDailySnapshotCoreAsync(
            dbContext,
            activeAccountService,
            context.User.Id
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, view, notice);
    }

    public static async Task OpenSaveSnapshotModalAsync(ButtonInteractionContext context)
    {
        var modal = new ModalProperties(
            customId: DashboardCustomIds.SnapshotSaveModal,
            title: "Save Custom Snapshot"
        )
        {
            new LabelProperties(
                label: "Snapshot milestone name",
                component: new TextInputProperties(
                    customId: DashboardCustomIds.SnapshotSaveModalNameInput,
                    style: TextInputStyle.Short
                )
                {
                    MinLength = 1,
                    MaxLength = 50,
                    Placeholder = "e.g. pre-tournament"
                }
            )
        };

        await context.Interaction.SendResponseAsync(InteractionCallback.Modal(modal));
    }

    public static async Task SubmitSaveSnapshotModalAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabHttpClientService hoyolab,
        CardSnapshotService cardSnapshotService,
        ModalInteractionContext context
    )
    {
        var rawName = context.GetTextInputValue(DashboardCustomIds.SnapshotSaveModalNameInput) ?? string.Empty;
        var cleanName = rawName.Trim();

        if (cleanName.Length is < 1 or > 50)
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Snapshot name must be between 1 and 50 characters.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "You don't have an active HoYoLAB account. Link or select an account first.";
            });
            return;
        }

        var result = await CardSnapshotSlashCommand.SaveCustomSnapshotCoreAsync(
            hoyolab,
            cardSnapshotService,
            account,
            context.User.Id,
            cleanName
        );

        if (!result.Success)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = result.ErrorMessage!;
            });
            return;
        }

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(new EmbedProperties()
                .WithTitle("Snapshot Saved Successfully!")
                .WithColor(Color.Green.ToNetCordColor())
                .AddFields(
                    new EmbedFieldProperties().WithName("Snapshot Name").WithValue(cleanName).WithInline(),
                    new EmbedFieldProperties().WithName("Total Games").WithValue(result.TotalGames.ToString()).WithInline(),
                    new EmbedFieldProperties().WithName("Total Wins").WithValue(result.TotalWins.ToString()).WithInline()
                )
            );
        });
    }

    public static async Task DeleteSnapshotAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        CardSnapshotService cardSnapshotService,
        StringMenuInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var name = context.SelectedValues.FirstOrDefault() ?? string.Empty;
        var (_, notice) = await DeleteCustomSnapshotForUserAsync(
            activeAccountService,
            cardSnapshotService,
            context.User.Id,
            name
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.Snapshots, notice);
    }

    public static async Task ToggleDmReportAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        DiscordDailyReportService reportService,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var (_, notice) = await ToggleDmReportCoreAsync(
            reportService,
            activeAccountService,
            async userId => (await context.Client.Rest.GetDMChannelAsync(userId)).Id,
            context.User.Id
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.Snapshots, notice);
    }

    public static async Task HandleGuildReportActionAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        DiscordDailyReportService reportService,
        ButtonInteractionContext context
    )
    {
        if (context.Interaction.GuildId is not { } guildId)
        {
            await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);
            await RenderDashboardInPlaceAsync(
                dashboardService,
                context,
                UserDashboardView.Snapshots,
                "Server report subscriptions can only be configured inside a server."
            );
            return;
        }

        var result = await HandleGuildReportActionCoreAsync(
            reportService,
            activeAccountService,
            context.User.Id,
            guildId,
            context.Channel
        );

        if (result.PromptApprovedChannels is { Count: > 0 } && result.AccountId.HasValue)
        {
            var actionRow = new ActionRowProperties();
            foreach (var ch in result.PromptApprovedChannels.Take(5))
            {
                var chName = context.Guild?.Channels.TryGetValue(ch.Id, out var gChan) == true
                    ? $"#{gChan.Name}"
                    : "Report Channel";
                if (chName.Length > 22) chName = chName[..22];

                actionRow.Add(new ButtonProperties(
                    customId: DailyReportDestinationComponentInteraction.GetChannelCustomId(ch.Id, result.AccountId.Value),
                    label: $"Create Thread in {chName}",
                    style: ButtonStyle.Primary
                ));
            }

            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Select an approved channel to create your daily report thread:",
                    Flags = MessageFlags.Ephemeral,
                    Components = [actionRow]
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);
        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.Snapshots, result.Notice);
    }

    public static async Task ToggleTrackingAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        MatchTrackingProcessor trackingProcessor,
        MatchTrackingDestinationService destinationService,
        AppDbContext dbContext,
        ButtonInteractionContext context,
        int viewIndex
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var view = Enum.IsDefined(typeof(UserDashboardView), viewIndex)
            ? (UserDashboardView)viewIndex
            : UserDashboardView.MatchTracking;

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await RenderDashboardInPlaceAsync(
                dashboardService,
                context,
                view,
                "You do not have an active HoYoLAB account."
            );
            return;
        }

        string notice;
        if (account.IsMatchTrackingEnabled)
        {
            await TcgTrackSlashCommand.DisableTrackingCoreAsync(dbContext, account);
            notice = $"Periodic TCG match tracking is now **disabled** for UID `{account.GameRoleId}`.";
        }
        else
        {
            var enableResult = await TcgTrackSlashCommand.EnableTrackingCoreAsync(
                trackingProcessor,
                destinationService,
                context.Client.Rest,
                account,
                context.User.Id
            );

            notice = !enableResult.Success
                ? enableResult.ErrorMessage!
                : enableResult.DmBlockedWarning
                    ? $"Match tracking **enabled** for UID `{account.GameRoleId}` ({enableResult.BaselineCount} match(es) seeded). Direct Messages are blocked — enable DMs or subscribe an approved server channel."
                    : $"Match tracking **enabled** for UID `{account.GameRoleId}` ({enableResult.BaselineCount} baseline match(es) seeded).";
        }

        await RenderDashboardInPlaceAsync(dashboardService, context, view, notice);
    }

    public static async Task ToggleDmTrackingAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        MatchTrackingDestinationService destinationService,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        var (_, notice) = await ToggleDmTrackingCoreAsync(
            destinationService,
            activeAccountService,
            async userId => (await context.Client.Rest.GetDMChannelAsync(userId)).Id,
            context.User.Id
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.MatchTracking, notice);
    }

    public static async Task SelectMatchTrackingChannelAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        MatchTrackingDestinationService destinationService,
        StringMenuInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        if (context.Interaction.GuildId is not { } guildId)
        {
            await RenderDashboardInPlaceAsync(
                dashboardService,
                context,
                UserDashboardView.MatchTracking,
                "Server channel subscriptions can only be managed inside a server."
            );
            return;
        }

        if (!ulong.TryParse(context.SelectedValues.FirstOrDefault(), out var channelId))
        {
            await RenderDashboardInPlaceAsync(
                dashboardService,
                context,
                UserDashboardView.MatchTracking,
                "Invalid channel selection."
            );
            return;
        }

        var (_, notice) = await ToggleApprovedMatchChannelCoreAsync(
            destinationService,
            activeAccountService,
            context.User.Id,
            guildId,
            channelId
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.MatchTracking, notice);
    }

    public static async Task HandleGuildTrackingActionAsync(
        UserDashboardService dashboardService,
        ActiveHoyolabAccountService activeAccountService,
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(InteractionCallback.DeferredModifyMessage);

        if (context.Interaction.GuildId is not { } guildId)
        {
            await RenderDashboardInPlaceAsync(
                dashboardService,
                context,
                UserDashboardView.MatchTracking,
                "Server match-tracking subscriptions can only be managed inside a server."
            );
            return;
        }

        var (_, notice) = await HandleGuildTrackingActionCoreAsync(
            destinationService,
            reportService,
            activeAccountService,
            context.User.Id,
            guildId,
            context.Channel
        );

        await RenderDashboardInPlaceAsync(dashboardService, context, UserDashboardView.MatchTracking, notice);
    }

    public static async Task TriggerCardStatsAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabHttpClientService hoyolab,
        IServiceProvider serviceProvider,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "You do not have an active HoYoLAB account.";
            });
            return;
        }

        await using var result = await CardSlashCommand.ExecuteCardStatsImageForAccountAsync(
            hoyolab,
            serviceProvider,
            account
        );

        if (!result.Success || result.ImageStream == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.AddEmbeds(new EmbedProperties()
                    .WithTitle(result.ErrorTitle ?? "Error")
                    .WithDescription(result.ErrorMessage ?? "Failed to render card statistics.")
                    .WithColor(Color.Orange.ToNetCordColor())
                );
            });
            return;
        }

        const string fileName = "card-stats.png";
        var container = BuildCardStatsContainer(result.Nickname ?? account.GameRoleId, $"attachment://{fileName}");

        if (ShouldIncludeShareButton(context.Interaction.GuildId))
        {
            container.AddComponents(new ActionRowProperties
            {
                new ButtonProperties(
                    customId: DashboardCustomIds.ShareFollowUp("card", account.Id),
                    label: "Share to Channel",
                    style: ButtonStyle.Secondary
                )
            });
        }

        await context.Interaction.ModifyResponseAsync(m => m
            .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
            .AddAttachments(new AttachmentProperties(fileName, result.ImageStream))
            .AddComponents(container)
        );
    }

    public static async Task TriggerMatchStatsAsync(
        ActiveHoyolabAccountService activeAccountService,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        IMatchNotificationSender notificationSender,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "You do not have an active HoYoLAB account.";
            });
            return;
        }

        var summary = await trackedMatchService.GetStatsAsync(account.GameRoleId);
        var roleNames = await TcgTrackSlashCommand.TryGetRoleNamesMapAsync(cardRoleService);
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();

        var embeds = TcgTrackSlashCommand.BuildStatsEmbeds(account, summary, null, null, null, roleNames, emojis);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(embeds);
            if (ShouldIncludeShareButton(context.Interaction.GuildId))
            {
                m.AddComponents(BuildShareActionRow("mstats", account.Id));
            }
        });
    }

    public static async Task TriggerMatchHistoryAsync(
        ActiveHoyolabAccountService activeAccountService,
        TrackedMatchService trackedMatchService,
        IMatchNotificationSender notificationSender,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "You do not have an active HoYoLAB account.";
            });
            return;
        }

        var matches = await trackedMatchService.GetRecentHistoryAsync(account.GameRoleId, 10, null, false);
        var emojis = await notificationSender.GetApplicationEmojisMapAsync();
        var embed = TcgTrackSlashCommand.BuildHistoryEmbed(account, matches, null, false, emojis);

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(embed);
            if (ShouldIncludeShareButton(context.Interaction.GuildId))
            {
                m.AddComponents(BuildShareActionRow("mhist", account.Id));
            }
        });
    }

    public static async Task TriggerLiveReplaysAsync(
        ActiveHoyolabAccountService activeAccountService,
        HoyolabGcgBasicInfoService gcgBasicInfoService,
        HoyolabCardRoleService cardRoleService,
        ButtonInteractionContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await activeAccountService.GetActiveHoyolabAccountAsync(context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "You do not have an active HoYoLAB account.";
            });
            return;
        }

        var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();
        var authorize = new HoyolabAuthorize(account.HoyolabUserId, account.Token);

        var result = await TcgSlashCommand.BuildReplaysEmbedsAsync(
            gcgBasicInfoService,
            cardRoleService,
            emojis,
            account.Region,
            account.GameRoleId,
            authorize
        );

        if (!result.Success)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.AddEmbeds(new EmbedProperties()
                    .WithTitle("Error")
                    .WithDescription(result.ErrorMessage ?? "Failed to retrieve replays.")
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });
            return;
        }

        await context.Interaction.ModifyResponseAsync(m =>
        {
            m.AddEmbeds(result.Embeds);
            if (ShouldIncludeShareButton(context.Interaction.GuildId))
            {
                m.AddComponents(BuildShareActionRow("replays", account.Id));
            }
        });
    }

    public static async Task OpenDeckDecodeModalAsync(ButtonInteractionContext context)
    {
        var modal = new ModalProperties(
            customId: DashboardCustomIds.DeckDecodeModal,
            title: "Decode Deck Sharing Code"
        )
        {
            new LabelProperties(
                label: "Deck sharing code",
                component: new TextInputProperties(
                    customId: DashboardCustomIds.DeckDecodeModalCodeInput,
                    style: TextInputStyle.Short
                )
                {
                    MinLength = 1,
                    MaxLength = 120,
                    Placeholder = "Paste your Genius Invokation deck sharing code"
                }
            )
        };

        await context.Interaction.SendResponseAsync(InteractionCallback.Modal(modal));
    }

    public static async Task SubmitDeckDecodeModalAsync(
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        ModalInteractionContext context
    )
    {
        var sharingCode = (context.GetTextInputValue(DashboardCustomIds.DeckDecodeModalCodeInput) ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(sharingCode))
        {
            await context.Interaction.SendResponseAsync(
                InteractionCallback.Message(new InteractionMessageProperties
                {
                    Content = "Please provide a valid deck sharing code.",
                    Flags = MessageFlags.Ephemeral
                })
            );
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var locale = BotLocale.Normalize(context.Interaction.UserLocale);
        var cardLang = BotLocale.ToHoyolabLanguage(locale);
        await using var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
            decoder,
            deckImageCreatorCollection,
            sharingCode,
            SharingDecodeType.ImageGameBackground,
            SharingCodeValidationRuleType.Playable,
            cardLang,
            emojis
        );

        if (!renderResult.Success || renderResult.ImageStream == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.AddEmbeds(new EmbedProperties()
                    .WithTitle("Invalid sharing code")
                    .WithDescription(renderResult.ErrorMessage ?? "Could not decode sharing code.")
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });
            return;
        }

        const string fileName = "deck.png";
        var actionRow = new ActionRowProperties
        {
            CopySharingCodeComponentInteraction.CreateCopySharingCodeButton(sharingCode)
        };

        if (ShouldIncludeShareButton(context.Interaction.GuildId) && sharingCode.Length <= 80)
        {
            actionRow.Add(new ButtonProperties(
                customId: $"{DashboardCustomIds.ShareDeckButton}:{sharingCode}",
                label: "Share to Channel",
                style: ButtonStyle.Secondary
            ));
        }

        var container = new ComponentContainerProperties()
            .WithAccentColor(Color.Purple.ToNetCordColor())
            .AddComponents(
                new TextDisplayProperties($"## {renderResult.Title}"),
                new MediaGalleryProperties().AddItems(
                    new MediaGalleryItemProperties(new ComponentMediaProperties($"attachment://{fileName}"))
                ),
                new TextDisplayProperties($"`{sharingCode}`"),
                actionRow
            );

        await context.Interaction.ModifyResponseAsync(m => m
            .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
            .AddAttachments(new AttachmentProperties(fileName, renderResult.ImageStream))
            .AddComponents(container)
        );
    }

    public static async Task ShareFollowUpAsync(
        AppDbContext dbContext,
        HoyolabHttpClientService hoyolab,
        TrackedMatchService trackedMatchService,
        HoyolabCardRoleService cardRoleService,
        HoyolabGcgBasicInfoService gcgBasicInfoService,
        IMatchNotificationSender notificationSender,
        IServiceProvider serviceProvider,
        ButtonInteractionContext context,
        string kind,
        Guid accountId
    )
    {
        if (!ShouldIncludeShareButton(context.Interaction.GuildId))
        {
            await context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties
            {
                Content = "Sharing is only available inside a server channel.",
                Flags = MessageFlags.Ephemeral
            }));
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var account = await ResolveOwnedAccountAsync(dbContext, accountId, context.User.Id);
        if (account == null)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "Account not found or does not belong to you.";
            });
            return;
        }

        try
        {
            switch (kind)
            {
                case "card":
                    await using (var result = await CardSlashCommand.ExecuteCardStatsImageForAccountAsync(hoyolab, serviceProvider, account))
                    {
                        if (!result.Success || result.ImageStream == null)
                        {
                            await context.Interaction.ModifyResponseAsync(m => m.Content = result.ErrorMessage ?? "No card stats available to share.");
                            return;
                        }

                        const string fileName = "card-stats.png";
                        await context.Client.Rest.SendMessageAsync(context.Channel.Id, new MessageProperties
                        {
                            Flags = MessageFlags.IsComponentsV2,
                            Attachments = [new AttachmentProperties(fileName, result.ImageStream)],
                            Components = [BuildCardStatsContainer(result.Nickname ?? account.GameRoleId, $"attachment://{fileName}")]
                        });
                    }
                    break;

                case "mstats":
                    var summary = await trackedMatchService.GetStatsAsync(account.GameRoleId);
                    var roleNames = await TcgTrackSlashCommand.TryGetRoleNamesMapAsync(cardRoleService);
                    var mEmojis = await notificationSender.GetApplicationEmojisMapAsync();
                    var statEmbeds = TcgTrackSlashCommand.BuildStatsEmbeds(account, summary, null, null, null, roleNames, mEmojis);
                    await context.Client.Rest.SendMessageAsync(context.Channel.Id, new MessageProperties
                    {
                        Embeds = statEmbeds
                    });
                    break;

                case "mhist":
                    var matches = await trackedMatchService.GetRecentHistoryAsync(account.GameRoleId, 10, null, false);
                    var hEmojis = await notificationSender.GetApplicationEmojisMapAsync();
                    var histEmbed = TcgTrackSlashCommand.BuildHistoryEmbed(account, matches, null, false, hEmojis);
                    await context.Client.Rest.SendMessageAsync(context.Channel.Id, new MessageProperties
                    {
                        Embeds = [histEmbed]
                    });
                    break;

                case "replays":
                    var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
                    var rEmojis = appEmojis.ToSafeEmojiDictionary();
                    var replayResult = await TcgSlashCommand.BuildReplaysEmbedsAsync(
                        gcgBasicInfoService,
                        cardRoleService,
                        rEmojis,
                        account.Region,
                        account.GameRoleId,
                        new HoyolabAuthorize(account.HoyolabUserId, account.Token)
                    );
                    if (!replayResult.Success)
                    {
                        await context.Interaction.ModifyResponseAsync(m => m.Content = replayResult.ErrorMessage ?? "Failed to fetch replays.");
                        return;
                    }
                    await context.Client.Rest.SendMessageAsync(context.Channel.Id, new MessageProperties
                    {
                        Embeds = replayResult.Embeds
                    });
                    break;

                default:
                    await context.Interaction.ModifyResponseAsync(m => m.Content = "Unknown share action.");
                    return;
            }

            await context.Interaction.ModifyResponseAsync(m => m.Content = "Shared to this channel.");
        }
        catch (RestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "The bot lacks permissions to post messages or attach files in this channel.";
            });
        }
    }

    public static async Task ShareDeckAsync(
        HoyolabDecoder decoder,
        DeckImageCreatorCollection deckImageCreatorCollection,
        ButtonInteractionContext context,
        string sharingCode
    )
    {
        if (!ShouldIncludeShareButton(context.Interaction.GuildId))
        {
            await context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties
            {
                Content = "Sharing is only available inside a server channel.",
                Flags = MessageFlags.Ephemeral
            }));
            return;
        }

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        try
        {
            var appEmojis = await context.Client.Rest.GetApplicationEmojisAsync(context.Client.Id);
            var emojis = appEmojis.ToSafeEmojiDictionary();

            var locale = BotLocale.Normalize(context.Interaction.UserLocale);
            var cardLang = BotLocale.ToHoyolabLanguage(locale);
            await using var renderResult = await DeckSlashCommand.DecodeAndRenderDeckAsync(
                decoder,
                deckImageCreatorCollection,
                sharingCode,
                SharingDecodeType.ImageGameBackground,
                SharingCodeValidationRuleType.Playable,
                cardLang,
                emojis
            );

            if (!renderResult.Success || renderResult.ImageStream == null)
            {
                await context.Interaction.ModifyResponseAsync(m => m.Content = renderResult.ErrorMessage ?? "Invalid sharing code.");
                return;
            }

            const string fileName = "deck.png";
            await context.Client.Rest.SendMessageAsync(context.Channel.Id, new MessageProperties
            {
                Flags = MessageFlags.IsComponentsV2,
                Attachments = [new AttachmentProperties(fileName, renderResult.ImageStream)],
                Components =
                [
                    new ComponentContainerProperties()
                        .WithAccentColor(Color.Purple.ToNetCordColor())
                        .AddComponents(
                            new TextDisplayProperties($"## {renderResult.Title}"),
                            new MediaGalleryProperties().AddItems(
                                new MediaGalleryItemProperties(new ComponentMediaProperties($"attachment://{fileName}"))
                            ),
                            new TextDisplayProperties($"`{sharingCode}`"),
                            new ActionRowProperties([CopySharingCodeComponentInteraction.CreateCopySharingCodeButton(sharingCode)])
                        )
                ]
            });

            await context.Interaction.ModifyResponseAsync(m => m.Content = "Deck shared to this channel.");
        }
        catch (RestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            await context.Interaction.ModifyResponseAsync(m =>
            {
                m.Content = "The bot lacks permissions to post messages or attach files in this channel.";
            });
        }
    }

    internal static bool ShouldIncludeShareButton(ulong? guildId) => guildId is > 0;

    internal static async Task<HoyolabAccount?> ResolveOwnedAccountAsync(
        AppDbContext dbContext,
        Guid accountId,
        ulong discordUserId
    )
    {
        return await dbContext.HoyolabAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == accountId && x.DiscordUserId == discordUserId);
    }

    internal static async Task<(bool Success, string Notice)> ToggleDailySnapshotCoreAsync(
        AppDbContext dbContext,
        ActiveHoyolabAccountService activeAccountService,
        ulong discordUserId
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        var nextState = !account.IsDailySnapshotEnabled;
        await CardSnapshotSlashCommand.SetDailySnapshotEnabledCoreAsync(dbContext, account, nextState);
        return (true, $"Automatic daily snapshot capture for UID `{account.GameRoleId}` is now **{(nextState ? "enabled" : "disabled")}**.");
    }

    internal static async Task<(bool Success, string Notice)> DeleteCustomSnapshotForUserAsync(
        ActiveHoyolabAccountService activeAccountService,
        CardSnapshotService cardSnapshotService,
        ulong discordUserId,
        string name
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        var cleanName = name.Trim();
        var result = await CardSnapshotSlashCommand.DeleteCustomSnapshotCoreAsync(
            cardSnapshotService,
            account.GameRoleId,
            discordUserId,
            cleanName
        );

        return result.Success
            ? (true, $"Deleted custom snapshot `{cleanName}`.")
            : (false, result.ErrorMessage!);
    }

    internal static async Task<(bool Success, string Notice)> ToggleDmReportCoreAsync(
        DiscordDailyReportService reportService,
        ActiveHoyolabAccountService activeAccountService,
        Func<ulong, Task<ulong>> resolveDmChannelIdAsync,
        ulong discordUserId
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        var existingDm = await reportService.FindDmSubscriptionAsync(discordUserId, account.Id);
        if (existingDm != null)
        {
            await reportService.UnsubscribeThreadAsync(existingDm.ThreadId, account.Id);
            return (true, $"Unsubscribed Direct Messages from daily reports for UID `{account.GameRoleId}`.");
        }

        if (!account.IsDailySnapshotEnabled)
        {
            return (false, "Enable Daily Snapshot first before subscribing to daily reports.");
        }

        ulong dmChannelId;
        try
        {
            dmChannelId = await resolveDmChannelIdAsync(discordUserId);
        }
        catch (RestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            return (false, DmBlockedMessage);
        }

        await reportService.SubscribeDmAsync(dmChannelId, discordUserId, account.Id);
        return (true, $"Subscribed UID `{account.GameRoleId}` to daily reports in your Direct Messages.");
    }

    internal sealed record GuildReportActionResult(
        bool Success,
        string? Notice,
        Guid? AccountId = null,
        IReadOnlyList<DiscordDailyReportChannel>? PromptApprovedChannels = null
    );

    internal static async Task<GuildReportActionResult> HandleGuildReportActionCoreAsync(
        DiscordDailyReportService reportService,
        ActiveHoyolabAccountService activeAccountService,
        ulong discordUserId,
        ulong guildId,
        Channel channel
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return new GuildReportActionResult(false, "You do not have an active HoYoLAB account.");

        if (channel is GuildThread thread)
        {
            if (thread.OwnerId != discordUserId && !await reportService.IsUserSubscriberAsync(thread.Id, discordUserId))
            {
                return new GuildReportActionResult(false, "Only the creator, owner, or subscriber of this thread can manage daily report subscriptions.");
            }

            var existingSubs = await reportService.GetActiveSubscriptionsForAccountAsync(account.Id);
            if (existingSubs.Any(s => s.ThreadId == thread.Id))
            {
                await reportService.UnsubscribeThreadAsync(thread.Id, account.Id);
                return new GuildReportActionResult(true, $"Unsubscribed UID `{account.GameRoleId}` from daily reports in <#{thread.Id}>.");
            }

            if (!account.IsDailySnapshotEnabled)
            {
                return new GuildReportActionResult(false, "Enable Daily Snapshot first before subscribing to daily reports.");
            }

            if (!await reportService.IsApprovedParentChannelAsync(thread.ParentId))
            {
                return new GuildReportActionResult(false, "This thread's parent channel is not registered as an approved daily report channel.");
            }

            await reportService.SubscribeThreadAsync(thread.Id, guildId, discordUserId, account.Id);
            return new GuildReportActionResult(true, $"Subscribed UID `{account.GameRoleId}` to daily reports in <#{thread.Id}>.");
        }

        if (!account.IsDailySnapshotEnabled)
            return new GuildReportActionResult(false, "Enable Daily Snapshot first before subscribing to daily reports.");

        var existingGuildSub = await reportService.FindSubscriptionInGuildAsync(guildId, account.Id);
        if (existingGuildSub != null)
        {
            return new GuildReportActionResult(false, $"UID `{account.GameRoleId}` is already subscribed in this server at <#{existingGuildSub.ThreadId}>.");
        }

        var approvedChannels = await reportService.GetReportChannelsByGuildAsync(guildId);
        if (approvedChannels.Count == 0)
        {
            return new GuildReportActionResult(false, "No approved daily report channels are configured for this server.");
        }

        return new GuildReportActionResult(true, null, account.Id, approvedChannels);
    }

    internal static async Task<(bool Success, string Notice)> ToggleDmTrackingCoreAsync(
        MatchTrackingDestinationService destinationService,
        ActiveHoyolabAccountService activeAccountService,
        Func<ulong, Task<ulong>> resolveDmChannelIdAsync,
        ulong discordUserId
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        var activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(account.Id);
        var existingDm = activeDestinations.FirstOrDefault(d => d.GuildId == 0 || d.DestinationType == MatchTrackingDestinationType.DirectMessage);

        if (existingDm != null)
        {
            await destinationService.UnsubscribeDestinationAsync(existingDm.DestinationId, account.Id);
            return (true, $"Unsubscribed Direct Messages from match notifications for UID `{account.GameRoleId}`.");
        }

        if (!account.IsMatchTrackingEnabled)
        {
            return (false, $"Account UID `{account.GameRoleId}` does not have match tracking enabled. Enable Match Tracking first.");
        }

        ulong dmChannelId;
        try
        {
            dmChannelId = await resolveDmChannelIdAsync(discordUserId);
        }
        catch (RestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            return (false, DmBlockedMessage);
        }

        await destinationService.SubscribeDmAsync(dmChannelId, discordUserId, account.Id);
        return (true, $"Subscribed match notifications for UID `{account.GameRoleId}` to your Direct Messages.");
    }

    internal static async Task<(bool Success, string Notice)> HandleGuildTrackingActionCoreAsync(
        MatchTrackingDestinationService destinationService,
        DiscordDailyReportService reportService,
        ActiveHoyolabAccountService activeAccountService,
        ulong discordUserId,
        ulong guildId,
        Channel channel
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        var activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(account.Id);
        var isSubscribedHere = activeDestinations.Any(d => d.GuildId == guildId && d.DestinationId == channel.Id);

        if (isSubscribedHere)
        {
            var msg = await TcgTrackSlashCommand.UnsubscribeGuildTargetAsync(
                destinationService,
                reportService,
                account,
                discordUserId,
                guildId,
                channel
            );
            return (true, msg);
        }

        if (!account.IsMatchTrackingEnabled)
        {
            return (false, $"Account UID `{account.GameRoleId}` does not have match tracking enabled. Enable Match Tracking first.");
        }

        var subMsg = await TcgTrackSlashCommand.SubscribeGuildTargetAsync(
            destinationService,
            reportService,
            account,
            discordUserId,
            guildId,
            channel
        );
        return (true, subMsg);
    }

    internal static async Task<(bool Success, string Notice)> ToggleApprovedMatchChannelCoreAsync(
        MatchTrackingDestinationService destinationService,
        ActiveHoyolabAccountService activeAccountService,
        ulong discordUserId,
        ulong guildId,
        ulong channelId
    )
    {
        var account = await activeAccountService.GetActiveHoyolabAccountAsync(discordUserId);
        if (account == null)
            return (false, "You do not have an active HoYoLAB account.");

        if (!account.IsMatchTrackingEnabled)
            return (false, $"Account UID `{account.GameRoleId}` does not have match tracking enabled. Enable Match Tracking first.");

        var isApproved = await destinationService.IsApprovedMatchChannelAsync(channelId, guildId);
        if (!isApproved)
            return (false, "The selected channel is no longer registered as an approved match-tracking channel.");

        var activeDestinations = await destinationService.GetActiveDestinationsForAccountAsync(account.Id);
        var isSubscribed = activeDestinations.Any(d => d.GuildId == guildId && d.DestinationId == channelId);

        if (isSubscribed)
        {
            await destinationService.UnsubscribeDestinationAsync(channelId, account.Id);
            return (true, $"Successfully unsubscribed match notifications for UID `{account.GameRoleId}` from <#{channelId}>.");
        }

        await destinationService.SubscribeChannelAsync(channelId, guildId, discordUserId, account.Id);
        return (true, $"Successfully subscribed match notifications for UID `{account.GameRoleId}` ({account.Region}) to <#{channelId}>.");
    }

    private static Task RenderDashboardInPlaceAsync(
        UserDashboardService dashboardService,
        ButtonInteractionContext context,
        UserDashboardView view,
        string? statusNotice = null,
        IBotLocaleResolver? localeResolver = null,
        IBotLocalizer? localizer = null
    ) => RenderDashboardInPlaceAsync(
        dashboardService,
        context.Interaction,
        context.User.Id,
        context.Channel.Id,
        context.Client,
        view,
        statusNotice,
        localeResolver,
        localizer
    );

    private static Task RenderDashboardInPlaceAsync(
        UserDashboardService dashboardService,
        StringMenuInteractionContext context,
        UserDashboardView view,
        string? statusNotice = null,
        IBotLocaleResolver? localeResolver = null,
        IBotLocalizer? localizer = null
    ) => RenderDashboardInPlaceAsync(
        dashboardService,
        context.Interaction,
        context.User.Id,
        context.Channel.Id,
        context.Client,
        view,
        statusNotice,
        localeResolver,
        localizer
    );

    private static async Task RenderDashboardInPlaceAsync(
        UserDashboardService dashboardService,
        MessageComponentInteraction interaction,
        ulong userId,
        ulong channelId,
        NetCord.Gateway.GatewayClient client,
        UserDashboardView view,
        string? statusNotice,
        IBotLocaleResolver? localeResolver = null,
        IBotLocalizer? localizer = null
    )
    {
        var state = await dashboardService.GetDashboardStateAsync(
            discordUserId: userId,
            guildId: interaction.GuildId,
            channelId: channelId
        );

        var resolvedLocale = localeResolver is not null
            ? await localeResolver.ResolveInteractionAsync(userId, interaction.GuildId, interaction.UserLocale)
            : BotLocale.Normalize(state.PreferredLocale ?? interaction.UserLocale);

        var mentions = view == UserDashboardView.Lookup
            ? await DashboardSlashCommand.TryGetCommandMentionsAsync(client.Rest, client.Id)
            : DashboardCommandMentions.Fallback;

        var displayNames = DashboardDisplayNames.FromGateway(client, interaction.GuildId);

        var components = UserDashboardComponentBuilder.BuildDashboardComponents(
            state,
            view,
            mentions,
            statusNotice,
            displayNames,
            localizer,
            resolvedLocale
        );

        await interaction.ModifyResponseAsync(m =>
        {
            m.Flags = MessageFlags.Ephemeral | MessageFlags.IsComponentsV2;
            m.Content = null;
            m.Embeds = [];
            m.Components = components;
        });
    }

    private static ComponentContainerProperties BuildCardStatsContainer(string nickname, string attachmentUrl)
        => new ComponentContainerProperties()
            .WithAccentColor(Color.Purple.ToNetCordColor())
            .AddComponents(
                new TextDisplayProperties($"## {nickname} — Card Statistics"),
                new MediaGalleryProperties().AddItems(
                    new MediaGalleryItemProperties(new ComponentMediaProperties(attachmentUrl))
                )
            );

    private static ActionRowProperties BuildShareActionRow(string kind, Guid accountId)
        => new()
        {
            new ButtonProperties(
                customId: DashboardCustomIds.ShareFollowUp(kind, accountId),
                label: "Share to Channel",
                style: ButtonStyle.Secondary
            )
        };
}
