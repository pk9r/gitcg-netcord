using GitcgNetCord.MainApp.Commands.ContextMenus;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Commands.Slash;
using NetCord;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Modules.Feats;

public static class CardCodeModule
{
    public static void AddCardCodeModule(this IHost host)
    {
        host.AddSlashCommand(
            name: "deck",
            description: "View cards from deck sharing code.",
            handler: DeckSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddSlashCommand(
            name: "deck-scan",
            description: "Scan an in-game exported Genius Invokation TCG deck image.",
            handler: DeckScanSlashCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddMessageCommand(
            name: ScanDeckImageMessageCommand.CommandName,
            handler: ScanDeckImageMessageCommand.ExecuteAsync
        ).AddContexts(
            InteractionContextType.Guild,
            InteractionContextType.BotDMChannel,
            InteractionContextType.DMChannel
        );

        host.AddComponentInteraction<ButtonInteractionContext>(
            customId: CopySharingCodeComponentInteraction.BaseCustomId,
            handler: CopySharingCodeComponentInteraction.ExecuteAsync
        );
        
        host.AddComponentInteraction<StringMenuInteractionContext>(
            customId: SelectDecksComponentInteraction.CustomId,
            handler: SelectDecksComponentInteraction.ExecuteAsync
        );
    }
}