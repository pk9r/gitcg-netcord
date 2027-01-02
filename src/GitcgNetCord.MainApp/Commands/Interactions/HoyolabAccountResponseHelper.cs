using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Localization;
using GitcgNetCord.MainApp.Extensions;
using HoyolabHttpClient.Responses.GameRecordCard;
using NetCord;
using NetCord.Rest;

namespace GitcgNetCord.MainApp.Commands.Interactions;

public static class HoyolabAccountResponseHelper
{
    private static readonly IBotLocalizer DefaultLocalizer = new JsonBotLocalizer();

    public static (EmbedProperties Embed, ActionRowProperties Components) CreateAccountAddedResponse(
        GameRecord gameRecord,
        Guid addedAccountId,
        IBotLocalizer? localizer = null,
        string? locale = null
    )
    {
        var loc = localizer ?? DefaultLocalizer;
        var resolvedLocale = BotLocale.Normalize(locale);

        var embed = new EmbedProperties()
            .WithTitle(loc.Get(resolvedLocale, "hoyolab.account_added_title"))
            .WithColor(System.Drawing.Color.Green.ToNetCordColor())
            .WithDescription(loc.Format(
                resolvedLocale,
                "hoyolab.account_added_prompt",
                ("nickname", gameRecord.Nickname),
                ("uid", gameRecord.GameRoleId),
                ("region", gameRecord.RegionName)
            ))
            .AddFields(
                new EmbedFieldProperties().WithName("UID").WithValue(gameRecord.GameRoleId).WithInline(),
                new EmbedFieldProperties().WithName("Server").WithValue(gameRecord.Region).WithInline()
            );

        var components = new ActionRowProperties
        {
            new ButtonProperties(
                customId: DailySnapshotPromptComponentInteraction.GetEnableCustomId(addedAccountId),
                label: loc.Get(resolvedLocale, "hoyolab.btn_enable_snapshot"),
                style: ButtonStyle.Success
            ),
            new ButtonProperties(
                customId: DailySnapshotPromptComponentInteraction.SkipCustomId,
                label: loc.Get(resolvedLocale, "hoyolab.btn_maybe_later"),
                style: ButtonStyle.Secondary
            )
        };

        return (embed, components);
    }
}
