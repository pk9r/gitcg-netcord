using System.Collections.Immutable;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using HoyolabHttpClient;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Commands.Slash;

public static class TcgSlashCommand
{
    public static async Task ExecuteAsync(
        IServiceProvider serviceProvider,
        ApplicationCommandContext context,
        [
            SlashCommandParameter(
                Description = "Genshin Impact UID. Default will be auto-detected from your Hoyolab account."
            )
        ]
        string uid = "",
        [
            SlashCommandParameter(
                Description = "Server. Default will be auto-detected.",
                AutocompleteProviderType = typeof(ServerAutocompleteProvider)
            )
        ]
        string server = ""
    )
    {
        var gcgBasicInfoService = serviceProvider
            .GetRequiredService<HoyolabGcgBasicInfoService>();
        var activeHoyolabAccountService = serviceProvider
            .GetRequiredService<ActiveHoyolabAccountService>();
        var cardRoleService = serviceProvider
            .GetRequiredService<HoyolabCardRoleService>();

        await context.Interaction.SendResponseAsync(
            InteractionCallback.DeferredMessage()
        );

        var hoyolabAccount = await activeHoyolabAccountService
            .GetActiveHoyolabAccountAsync(context.User.Id);

        var commands = await context.Client.Rest
            .GetGlobalApplicationCommandsAsync(context.Client.Id);
            
        var accountCommand = commands
            .FirstOrDefault(x => x.Name == "hoyolab");
        var commandMention = accountCommand != null
            ? $"</hoyolab list:{accountCommand.Id}>"
            : "`/hoyolab list`";
        
        if (hoyolabAccount == null && string.IsNullOrWhiteSpace(uid))
        {
            
            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.AddEmbeds(new EmbedProperties()
                    .WithTitle("Error")
                    .WithDescription(
                        $"""
                        You must have a Hoyolab account linked to your Discord account, or provide a UID.
                        Please use the {commandMention} command to link your Hoyolab account.
                        Alternatively, you can provide a UID directly.
                        """
                    )
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });
            
            return;
        }
        
        HoyolabAuthorize? authorize = null;
        if (hoyolabAccount != null)
        {
            authorize = new HoyolabAuthorize(
                HoyolabUserId: hoyolabAccount.HoyolabUserId,
                Token: hoyolabAccount.Token
            );

            if (string.IsNullOrWhiteSpace(uid))
                uid = hoyolabAccount.GameRoleId;

            if (string.IsNullOrWhiteSpace(server))
                server = hoyolabAccount.Region;
        }

        server = GetServerValue(server, uid);

        var appEmojis = await context.Client.Rest
            .GetApplicationEmojisAsync(context.Client.Id);
        var emojis = appEmojis.ToSafeEmojiDictionary();

        var replayResult = await BuildReplaysEmbedsAsync(
            gcgBasicInfoService,
            cardRoleService,
            emojis,
            server,
            uid,
            authorize
        );

        if (!replayResult.Success)
        {
            await context.Interaction.ModifyResponseAsync(message =>
            {
                message.AddEmbeds(new EmbedProperties()
                    .WithTitle("Error")
                    .WithDescription(
                        $"""
                         {replayResult.ErrorMessage}
                         If the UID is your own, use the command {accountCommand} to set up your Hoyolab account.
                         """)
                    .WithColor(Color.Red.ToNetCordColor())
                );
            });

            return;
        }

        await context.Interaction.ModifyResponseAsync(message =>
        {
            message.AddEmbeds(replayResult.Embeds);
        });
    }

    internal static async Task<(bool Success, IReadOnlyList<EmbedProperties> Embeds, string? ErrorMessage)> BuildReplaysEmbedsAsync(
        HoyolabGcgBasicInfoService gcgBasicInfoService,
        HoyolabCardRoleService cardRoleService,
        IReadOnlyDictionary<string, NetCord.ApplicationEmoji> emojis,
        string server,
        string uid,
        HoyolabAuthorize? authorize
    )
    {
        var greenColor = Color.Green.ToNetCordColor();
        var redColor = Color.Red.ToNetCordColor();

        HoyolabHttpClient.Responses.GcgBasicInfo.Data info;
        try
        {
            info = await gcgBasicInfoService
                .GetGcgBasicInfoAsync(server, uid, authorize);
        }
        catch (Exception e)
        {
            return (false, [], e.Message);
        }

        var cardRoles = await cardRoleService.GetCardRolesAsync();

        var embeds = info.Replays.Select(x => new EmbedProperties()
            .WithColor(x.IsWin ? greenColor : redColor)
            .WithTitle(x.MatchType)
            .AddFields(
                new EmbedFieldProperties()
                    .WithName(
                        $"{GetRoleEmojis(x.Self.Linups)} - " +
                        $"{x.Self.Name}"),
                new EmbedFieldProperties()
                    .WithName(x.IsWin ? "Victory" : "Defeat"),
                new EmbedFieldProperties()
                    .WithName(
                        $"{GetRoleEmojis(x.Opposite.Linups)} - " +
                        $"{x.Opposite.Name}")
            )
            .WithFooter(new EmbedFooterProperties()
                .WithText(
                    $"{x.MatchTime.Year}/{x.MatchTime.Month:00}/{x.MatchTime.Day:00} " +
                    $"{x.MatchTime.Hour:00}:{x.MatchTime.Minute:00}"
                )
            )
        ).ToList();

        return (true, embeds, null);

        string GetRoleEmojis(IEnumerable<string> s)
        {
            var roles = s.Select(url => cardRoles.Roles
                .FirstOrDefault(x => x.Basic.IconSmall == url)
            );
            var ids = roles.Select(x => x?.Basic.ItemId.ToString());
            return string.Join(
                separator: " ",
                values: ids.Select(id => emojis.GetEmojiOrFallback(id))
            );
        }
    }

    private static string GetServerValue(
        string server, string uid
    )
    {
        if (!string.IsNullOrWhiteSpace(server))
            return server;

        var serverMap = new Dictionary<char, string>
        {
            ['6'] = "os_usa", //
            ['7'] = "os_euro", //
            ['8'] = "os_asia" //
        };

        return uid.Length switch
        {
            9 => serverMap[uid[0]],
            10 => serverMap[uid[1]],
            _ => server
        };
    }
}