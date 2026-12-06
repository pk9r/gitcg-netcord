using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Determines whether a match type is eligible for statistical tracking based on a configured whitelist.
/// </summary>
public class MatchTypeWhitelistFilter(IOptions<MatchTrackingOptions> options)
{
    private readonly HashSet<string> _whitelistedModes = new(
        options.Value.WhitelistedMatchTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim()),
        StringComparer.OrdinalIgnoreCase
    );

    public bool IsWhitelisted(string? matchType)
    {
        if (string.IsNullOrWhiteSpace(matchType))
            return false;

        return _whitelistedModes.Contains(matchType.Trim());
    }
}
