namespace GitcgNetCord.Core.Localization;

public interface IBotLocalizer
{
    string Get(string? locale, string key);

    string Format(string? locale, string key, params (string Name, object? Value)[] args);

    IReadOnlyDictionary<string, string> GetCatalog(string locale);
}
