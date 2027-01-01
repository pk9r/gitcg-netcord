using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgSharp.Shared.DeckScanning;
using HoyolabHttpClient;

namespace GitcgNetCord.MainApp.Infrastructure.DeckScanning;

public sealed class HoyolabDeckCatalogProvider(
    HoyolabCardRoleService cardRoleService,
    HoyolabCardActionService cardActionService
) : IDeckCardCatalogProvider
{
    public async ValueTask<DeckCardCatalogSnapshot> GetCatalogAsync(
        string lang = "en-us",
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var rolesTask = cardRoleService.GetCardRolesAsync(lang);
        var actionsTask = cardActionService.GetCardActionsAsync(lang);

        await Task.WhenAll(rolesTask, actionsTask);

        var roleData = await rolesTask;
        var actionData = await actionsTask;

        var roles = roleData.Roles
            .Select(r => new DeckCardCatalogEntry(
                CardId: r.Basic.ItemId,
                Name: r.Basic.Name,
                IconUri: r.Basic.Icon,
                Kind: DeckCardKind.Role
            ))
            .ToArray();

        var actions = actionData.Actions
            .Select(a => new DeckCardCatalogEntry(
                CardId: a.Basic.ItemId,
                Name: a.Basic.Name,
                IconUri: a.Basic.Icon,
                Kind: DeckCardKind.Action
            ))
            .ToArray();

        return new DeckCardCatalogSnapshot(roles, actions);
    }
}

public sealed class HoyolabDeckCodeEncoder(
    HoyolabHttpClientService hoyolab
) : IDeckCodeEncoder
{
    public async ValueTask<string?> EncodeAsync(
        IReadOnlyList<int> roleCardIds,
        IReadOnlyList<int> actionCardIds,
        string lang = "en-us",
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await hoyolab.EncodeCardCodeAsync(
            roleCards: roleCardIds,
            actionCards: actionCardIds,
            lang: lang
        );

        return result.Code;
    }
}
