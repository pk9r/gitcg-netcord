using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Models;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class DashboardSlashCommand
{
    public static async Task ExecuteAsync(
        UserDashboardService dashboardService,
        ApplicationCommandContext context
    )
    {
        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage(MessageFlags.Ephemeral)
        );

        var state = await dashboardService.GetDashboardStateAsync(
            discordUserId: context.User.Id,
            guildId: context.Interaction.GuildId,
            channelId: context.Channel.Id
        );

        var mentions = await TryGetCommandMentionsAsync(context.Client.Rest, context.Client.Id);
        var displayNames = DashboardDisplayNames.FromGateway(context.Client as NetCord.Gateway.GatewayClient, context.Interaction.GuildId);
        var components = UserDashboardComponentBuilder.BuildDashboardComponents(
            state,
            UserDashboardView.Overview,
            mentions,
            displayNames: displayNames
        );

        await context.Interaction.ModifyResponseAsync(message => message
            .WithFlags(MessageFlags.Ephemeral | MessageFlags.IsComponentsV2)
            .AddComponents(components)
        );
    }

    internal static async Task<DashboardCommandMentions> TryGetCommandMentionsAsync(RestClient rest, ulong applicationId)
    {
        try
        {
            var commands = await rest.GetGlobalApplicationCommandsAsync(applicationId);
            return DashboardCommandMentions.FromCommands(commands);
        }
        catch
        {
            return DashboardCommandMentions.Fallback;
        }
    }
}
