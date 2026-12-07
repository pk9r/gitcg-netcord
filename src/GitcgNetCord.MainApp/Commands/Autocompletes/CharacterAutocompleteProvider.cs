using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using HoyolabHttpClient.Responses.CardRoles;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using CardRole = HoyolabHttpClient.Models.Role;

namespace GitcgNetCord.MainApp.Commands.Autocompletes;

public class CharacterAutocompleteProvider(
    HoyolabCardRoleService cardRoleService
) : IAutocompleteProvider<AutocompleteInteractionContext>
{
    public async ValueTask<IEnumerable<ApplicationCommandOptionChoiceProperties>?> GetChoicesAsync(
        ApplicationCommandInteractionDataOption option,
        AutocompleteInteractionContext context
    )
    {
        List<Data> roleDatas =
        [
            await cardRoleService.GetCardRolesAsync(),
            await cardRoleService.GetCardRolesAsync("vi-vn")
        ];

        return BuildChoices(roleDatas.SelectMany(x => x.Roles), option.Value);
    }

    public static IEnumerable<ApplicationCommandOptionChoiceProperties> BuildChoices(
        IEnumerable<CardRole> roles,
        string? keyword
    )
    {
        var search = keyword?.Trim() ?? string.Empty;

        return roles
            .Where(x => x.Basic.ItemId > 0 && !string.IsNullOrWhiteSpace(x.Basic.Name))
            .DistinctBy(x => x.Basic.Name, StringComparer.OrdinalIgnoreCase)
            .Where(x => string.IsNullOrEmpty(search) ||
                        x.Basic.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => !string.IsNullOrEmpty(search) && x.Basic.Name.StartsWith(search, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(x => x.Basic.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new ApplicationCommandOptionChoiceProperties(x.Basic.Name, x.Basic.ItemId))
            .Take(25);
    }
}
