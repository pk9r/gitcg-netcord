namespace GitcgNetCord.Core.Localization;

public static class BotLocale
{
    public const string EnUs = "en-US";
    public const string ViVn = "vi-VN";
    public const string Auto = "auto";

    public static readonly IReadOnlyList<string> SupportedLocales = [EnUs, ViVn];

    public static string Normalize(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
            return EnUs;

        var trimmed = locale.Trim();
        if (trimmed.Equals("vi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("vi-", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("vi_", StringComparison.OrdinalIgnoreCase))
        {
            return ViVn;
        }

        return EnUs;
    }

    public static bool TryNormalizePreference(string? input, out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(input) ||
            input.Trim().Equals(Auto, StringComparison.OrdinalIgnoreCase))
        {
            normalized = null;
            return true;
        }

        var trimmed = input.Trim();
        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals(EnUs, StringComparison.OrdinalIgnoreCase))
        {
            normalized = EnUs;
            return true;
        }

        if (trimmed.Equals("vi", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals(ViVn, StringComparison.OrdinalIgnoreCase))
        {
            normalized = ViVn;
            return true;
        }

        normalized = null;
        return false;
    }

    public static bool IsSupportedPreference(string? value)
        => value is null || value is EnUs or ViVn;

    public static string ToHoyolabLanguage(string? resolvedLocale)
        => string.Equals(Normalize(resolvedLocale), ViVn, StringComparison.Ordinal)
            ? "vi-vn"
            : "en-us";

    public static string GetDisplayLabel(string? preference, IBotLocalizer localizer, string displayLocale)
        => preference switch
        {
            EnUs => "English (en-US)",
            ViVn => "Tiếng Việt (vi-VN)",
            _ => localizer.Get(displayLocale, "locale.auto")
        };

    public static string TranslateMatchType(IBotLocalizer localizer, string locale, string? matchType)
    {
        if (string.IsNullOrWhiteSpace(matchType))
            return localizer.Get(locale, "common.unknown");

        var key = matchType.Trim().ToLowerInvariant() switch
        {
            "matching mode" => "match_type.matching_mode",
            "arena" or "arena of champions" => "match_type.arena",
            "duel" => "match_type.duel",
            "teammate invitation" => "match_type.teammate_invitation",
            "heated battle mode" => "match_type.heated_battle",
            "co-op" or "coop" => "match_type.coop",
            "cat's tail gathering" => "match_type.cats_tail",
            _ => null
        };

        return key is not null ? localizer.Get(locale, key) : matchType;
    }
}
