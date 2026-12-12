using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using NetCord;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Modules.Feats;

public static class HoyolabGcgModule
{
    public static void AddHoyolabGcgModule(this IHost host)
    {
        host.AddSlashCommand(
            name: "tcg",
            description: "Show Genshin Impact TCG information.",
            handler: TcgSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddSlashCommand(
            name: "card",
            description: "Show Genshin Impact TCG card information.",
            handler: CardSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddSlashCommand(
            name: "tcg-card",
            description: "Information about a specific Genius Invokation card.",
            handler: TcgCardSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        var tcgTrackGroup = host.AddSlashCommandGroup(
            name: "tcg-track",
            description: "Automatically track TCG matches and view match-level statistics."
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        tcgTrackGroup.AddSubCommand(
            name: "enable",
            description: "Enable periodic TCG match tracking for your HoYoLAB account.",
            handler: TcgTrackSlashCommand.EnableAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "disable",
            description: "Disable periodic TCG match tracking for your HoYoLAB account.",
            handler: TcgTrackSlashCommand.DisableAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "subscribe",
            description: "Subscribe an approved channel, thread, or Direct Messages to match notifications.",
            handler: TcgTrackSlashCommand.SubscribeAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "unsubscribe",
            description: "Unsubscribe a channel, thread, or Direct Messages from match notifications.",
            handler: TcgTrackSlashCommand.UnsubscribeAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "destinations",
            description: "List your active TCG match notification destinations.",
            handler: TcgTrackSlashCommand.DestinationsAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "stats",
            description: "View tracked TCG match win-rate and character statistics.",
            handler: TcgTrackSlashCommand.StatsAsync
        );

        tcgTrackGroup.AddSubCommand(
            name: "history",
            description: "View recent tracked TCG matches and their inclusion status.",
            handler: TcgTrackSlashCommand.HistoryAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: MatchNotificationDeliveryService.ToggleStatsCustomId,
            handler: TcgTrackToggleComponentInteraction.ToggleAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: TcgTrackStatsComponentInteraction.TabCustomId,
            handler: TcgTrackStatsComponentInteraction.SwitchTabAsync
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: TcgTrackStatsComponentInteraction.RangeCustomId,
            handler: TcgTrackStatsComponentInteraction.SwitchRangeAsync
        );
    }
}
