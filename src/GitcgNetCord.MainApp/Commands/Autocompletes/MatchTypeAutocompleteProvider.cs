using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;

namespace GitcgNetCord.MainApp.Commands.Autocompletes;

public class MatchTypeAutocompleteProvider(
    AppDbContext dbContext,
    IOptions<MatchTrackingOptions> options
) : IAutocompleteProvider<AutocompleteInteractionContext>
{
    public async ValueTask<IEnumerable<ApplicationCommandOptionChoiceProperties>?> GetChoicesAsync(
        ApplicationCommandInteractionDataOption option,
        AutocompleteInteractionContext context
    )
    {
        var userGameUids = await dbContext.HoyolabAccounts
            .AsNoTracking()
            .Where(x => x.DiscordUserId == context.User.Id && x.GameRoleId != string.Empty)
            .Select(x => x.GameRoleId)
            .Distinct()
            .ToListAsync();

        var trackedModes = userGameUids.Count == 0
            ? []
            : await dbContext.TrackedMatches
                .AsNoTracking()
                .Where(x => userGameUids.Contains(x.GameUid) && x.MatchType != string.Empty)
                .Select(x => x.MatchType)
                .Distinct()
                .ToListAsync();

        var candidates = options.Value.WhitelistedMatchTypes
            .Concat(trackedModes);

        return BuildChoices(candidates, option.Value);
    }

    public static IEnumerable<ApplicationCommandOptionChoiceProperties> BuildChoices(
        IEnumerable<string> matchTypes,
        string? keyword
    )
    {
        var search = keyword?.Trim() ?? string.Empty;

        return matchTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(x => string.IsNullOrEmpty(search) ||
                        x.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => !string.IsNullOrEmpty(search) && x.StartsWith(search, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Select(x => new ApplicationCommandOptionChoiceProperties(x, x))
            .Take(25);
    }
}
