using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using NetCord;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Modules.Feats;

public static class DashboardModule
{
    public static void AddDashboardModule(this IHost host)
    {
        host.AddSlashCommand(
            name: "dashboard",
            description: "Open your interactive GitCG player status dashboard and feature hub.",
            handler: DashboardSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: DashboardCustomIds.NavMenu,
            handler: DashboardComponentInteraction.NavigateAsync
        );

        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: DashboardCustomIds.LanguageMenuPrefix,
            handler: DashboardComponentInteraction.SelectLanguageAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.RefreshPrefix,
            handler: DashboardComponentInteraction.RefreshAsync
        );

        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: DashboardCustomIds.AccountSwitchMenu,
            handler: DashboardComponentInteraction.SwitchAccountAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.SnapshotTogglePrefix,
            handler: DashboardComponentInteraction.ToggleDailySnapshotAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.SnapshotSaveButton,
            handler: DashboardComponentInteraction.OpenSaveSnapshotModalAsync
        );

        host.AddComponentInteraction<ModalInteractionContext>(
            customId: DashboardCustomIds.SnapshotSaveModal,
            handler: DashboardComponentInteraction.SubmitSaveSnapshotModalAsync
        );

        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: DashboardCustomIds.SnapshotDeleteMenu,
            handler: DashboardComponentInteraction.DeleteSnapshotAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ReportDmToggle,
            handler: DashboardComponentInteraction.ToggleDmReportAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ReportGuildAction,
            handler: DashboardComponentInteraction.HandleGuildReportActionAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.TrackingTogglePrefix,
            handler: DashboardComponentInteraction.ToggleTrackingAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.TrackingDmToggle,
            handler: DashboardComponentInteraction.ToggleDmTrackingAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.TrackingGuildAction,
            handler: DashboardComponentInteraction.HandleGuildTrackingActionAsync
        );

        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: DashboardCustomIds.TrackingChannelSelectMenu,
            handler: DashboardComponentInteraction.SelectMatchTrackingChannelAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ActionCardStats,
            handler: DashboardComponentInteraction.TriggerCardStatsAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ActionMatchStats,
            handler: DashboardComponentInteraction.TriggerMatchStatsAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ActionMatchHistory,
            handler: DashboardComponentInteraction.TriggerMatchHistoryAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ActionLiveReplays,
            handler: DashboardComponentInteraction.TriggerLiveReplaysAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ActionDeckModalButton,
            handler: DashboardComponentInteraction.OpenDeckDecodeModalAsync
        );

        host.AddComponentInteraction<ModalInteractionContext>(
            customId: DashboardCustomIds.DeckDecodeModal,
            handler: DashboardComponentInteraction.SubmitDeckDecodeModalAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.SharePrefix,
            handler: DashboardComponentInteraction.ShareFollowUpAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: DashboardCustomIds.ShareDeckButton,
            handler: DashboardComponentInteraction.ShareDeckAsync
        );
    }
}
